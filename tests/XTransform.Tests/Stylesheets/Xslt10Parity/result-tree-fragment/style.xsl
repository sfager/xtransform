<?xml version="1.0"?>
<xsl:stylesheet version="1.0" xmlns:xsl="http://www.w3.org/1999/XSL/Transform">
<xsl:output method="text"/>
<xsl:variable name="frag"><a>1</a><b>two</b></xsl:variable>
<xsl:template match="/"><xsl:value-of select="$frag"/>|<xsl:value-of select="string-length($frag)"/>|<xsl:value-of select="$frag = '1two'"/>|<xsl:value-of select="boolean($frag)"/>|<xsl:value-of select="number($frag)"/>|<xsl:copy-of select="$frag"/></xsl:template>
</xsl:stylesheet>
