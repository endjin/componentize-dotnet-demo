#!/usr/bin/env perl
# Minimal TCP server that replays an NMEA (.nm4) file line by line, for testing the AIS receiver
# without a live feed. Perl is used because it is preinstalled in the dev container.
#
# Usage: nmea-replay.pl <file> <port> [--once] [--interval <seconds>]
#   --once      send the file once to the first client, then close the connection and exit
#   --interval  delay between lines (default 0.2)
use strict;
use warnings;
use IO::Socket::INET;
use Time::HiRes qw(sleep);

my ($file, $port, @options) = @ARGV;
die "usage: $0 <file> <port> [--once] [--interval <seconds>]\n" unless $file && $port;

my $once = 0;
my $interval = 0.2;
while (my $option = shift @options) {
    if ($option eq '--once') { $once = 1 }
    elsif ($option eq '--interval') { $interval = shift @options }
    else { die "unknown option: $option\n" }
}

open my $fh, '<', $file or die "cannot open $file: $!\n";
my @lines = <$fh>;
close $fh;

$SIG{PIPE} = 'IGNORE';
my $server = IO::Socket::INET->new(LocalAddr => '127.0.0.1', LocalPort => $port, Listen => 1, ReuseAddr => 1)
    or die "cannot listen on port $port: $!\n";

while (my $client = $server->accept) {
    $client->autoflush(1);
    CLIENT: while (1) {
        for my $line (@lines) {
            print $client $line or last CLIENT;
            sleep $interval;
        }
        last if $once;
    }
    close $client;
    last if $once;
}
